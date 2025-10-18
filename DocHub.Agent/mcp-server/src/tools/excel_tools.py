"""
Excel tools for DocHub MCP Server
"""

import openpyxl
import json
from typing import Dict, Any, List
from pathlib import Path
from mcp.types import Tool, TextContent
from clients.dochub_client import DocHubClient
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class ExcelTools:
    """MCP tools for Excel operations"""
    
    def __init__(self, dochub_client: DocHubClient, config: Config):
        self.client = dochub_client
        self.config = config
    
    def get_tools(self) -> Dict[str, Tool]:
        """Get all Excel tools"""
        return {
            "read_excel_from_system": Tool(
                name="read_excel_from_system",
                description="Read and analyze Excel file from user's system",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "file_path": {"type": "string", "description": "Path to Excel file"},
                        "sheet_name": {"type": "string", "description": "Sheet name to read (optional, defaults to first sheet)"},
                        "max_rows": {"type": "integer", "description": "Maximum number of rows to read (optional, defaults to 100)"}
                    },
                    "required": ["file_path"]
                }
            ),
            "process_excel_data": Tool(
                name="process_excel_data",
                description="Upload and process Excel file in DocHub",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "file_path": {"type": "string", "description": "Path to Excel file"},
                        "letter_type_id": {"type": "string", "description": "Letter type definition ID"}
                    },
                    "required": ["token", "file_path", "letter_type_id"]
                }
            ),
            "get_employee_list": Tool(
                name="get_employee_list",
                description="Get employee list from processed Excel data",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "excel_upload_id": {"type": "string", "description": "Excel upload ID"}
                    },
                    "required": ["token", "excel_upload_id"]
                }
            ),
            "analyze_excel_structure": Tool(
                name="analyze_excel_structure",
                description="Analyze Excel file structure and suggest field mappings",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "file_path": {"type": "string", "description": "Path to Excel file"},
                        "sheet_name": {"type": "string", "description": "Sheet name to analyze (optional)"}
                    },
                    "required": ["file_path"]
                }
            )
        }
    
    async def read_excel_from_system(self, args: Dict[str, Any]) -> str:
        """Read Excel file from user's system"""
        try:
            file_path = args["file_path"]
            sheet_name = args.get("sheet_name")
            max_rows = args.get("max_rows", 100)
            
            # Check if file exists
            if not Path(file_path).exists():
                return f"Error: File not found at {file_path}"
            
            # Check file type
            if not self.config.is_allowed_file_type(file_path):
                return f"Error: File type not allowed. Allowed types: {', '.join(self.config.ALLOWED_FILE_TYPES)}"
            
            # Read Excel file
            workbook = openpyxl.load_workbook(file_path, read_only=True)
            
            # Get sheet
            if sheet_name:
                if sheet_name not in workbook.sheetnames:
                    return f"Error: Sheet '{sheet_name}' not found. Available sheets: {', '.join(workbook.sheetnames)}"
                worksheet = workbook[sheet_name]
            else:
                worksheet = workbook.active
            
            # Read data
            data = []
            headers = []
            
            for row_num, row in enumerate(worksheet.iter_rows(values_only=True), 1):
                if row_num > max_rows + 1:  # +1 for header
                    break
                
                if row_num == 1:
                    headers = [str(cell) if cell is not None else f"Column_{i+1}" for i, cell in enumerate(row)]
                else:
                    row_data = {}
                    for i, cell in enumerate(row):
                        if i < len(headers):
                            row_data[headers[i]] = str(cell) if cell is not None else ""
                    data.append(row_data)
            
            workbook.close()
            
            # Create summary
            summary = f"Excel file analysis:\n"
            summary += f"File: {Path(file_path).name}\n"
            summary += f"Sheet: {worksheet.title}\n"
            summary += f"Columns: {len(headers)}\n"
            summary += f"Rows (excluding header): {len(data)}\n"
            summary += f"Headers: {', '.join(headers)}\n\n"
            
            # Show sample data
            if data:
                summary += "Sample data (first 3 rows):\n"
                for i, row in enumerate(data[:3]):
                    summary += f"Row {i+1}: {json.dumps(row, indent=2)}\n"
            
            return summary
            
        except Exception as e:
            logger.error(f"Error reading Excel file: {str(e)}")
            return f"Error reading Excel file: {str(e)}"
    
    async def process_excel_data(self, args: Dict[str, Any]) -> str:
        """Process Excel data in DocHub"""
        try:
            token = args["token"]
            file_path = args["file_path"]
            letter_type_id = args["letter_type_id"]
            
            # Check if file exists
            if not Path(file_path).exists():
                return f"Error: File not found at {file_path}"
            
            # Upload Excel file
            upload_result = await self.client.upload_excel(token, file_path)
            excel_id = upload_result.get("id")
            
            if not excel_id:
                return "Error: Failed to upload Excel file"
            
            # Process Excel data
            process_result = await self.client.process_excel(token, excel_id, letter_type_id)
            
            return f"Excel file processed successfully. Excel ID: {excel_id}, Processing result: {process_result}"
            
        except Exception as e:
            logger.error(f"Error processing Excel data: {str(e)}")
            return f"Error processing Excel data: {str(e)}"
    
    async def get_employee_list(self, args: Dict[str, Any]) -> str:
        """Get employee list from processed Excel"""
        try:
            token = args["token"]
            excel_upload_id = args["excel_upload_id"]
            
            result = await self.client.get_excel_data(token, excel_upload_id)
            
            if isinstance(result, list):
                employees_summary = f"Found {len(result)} employees:\n"
                for i, employee in enumerate(result[:10]):  # Show first 10
                    name = employee.get('name', 'Unknown')
                    email = employee.get('email', 'No email')
                    employees_summary += f"{i+1}. {name} ({email})\n"
                
                if len(result) > 10:
                    employees_summary += f"... and {len(result) - 10} more employees"
                
                return employees_summary
            else:
                return f"Employee data: {result}"
            
        except Exception as e:
            logger.error(f"Error getting employee list: {str(e)}")
            return f"Error getting employee list: {str(e)}"
    
    async def analyze_excel_structure(self, args: Dict[str, Any]) -> str:
        """Analyze Excel file structure"""
        try:
            file_path = args["file_path"]
            sheet_name = args.get("sheet_name")
            
            # Check if file exists
            if not Path(file_path).exists():
                return f"Error: File not found at {file_path}"
            
            # Read Excel file
            workbook = openpyxl.load_workbook(file_path, read_only=True)
            
            # Get sheet
            if sheet_name:
                if sheet_name not in workbook.sheetnames:
                    return f"Error: Sheet '{sheet_name}' not found. Available sheets: {', '.join(workbook.sheetnames)}"
                worksheet = workbook[sheet_name]
            else:
                worksheet = workbook.active
            
            # Analyze structure
            headers = []
            sample_data = []
            
            for row_num, row in enumerate(worksheet.iter_rows(values_only=True), 1):
                if row_num == 1:
                    headers = [str(cell) if cell is not None else f"Column_{i+1}" for i, cell in enumerate(row)]
                elif row_num <= 4:  # Get 3 sample rows
                    row_data = [str(cell) if cell is not None else "" for cell in row]
                    sample_data.append(row_data)
                else:
                    break
            
            workbook.close()
            
            # Create analysis
            analysis = f"Excel Structure Analysis:\n"
            analysis += f"File: {Path(file_path).name}\n"
            analysis += f"Sheet: {worksheet.title}\n"
            analysis += f"Columns: {len(headers)}\n\n"
            
            analysis += "Column Analysis:\n"
            for i, header in enumerate(headers):
                analysis += f"{i+1}. {header}\n"
                if i < len(sample_data):
                    sample_values = [row[i] if i < len(row) else "" for row in sample_data]
                    analysis += f"   Sample values: {', '.join(sample_values[:3])}\n"
            
            # Suggest field mappings
            analysis += "\nSuggested Field Mappings:\n"
            email_fields = [h for h in headers if 'email' in h.lower()]
            name_fields = [h for h in headers if any(word in h.lower() for word in ['name', 'employee', 'person'])]
            
            if email_fields:
                analysis += f"Email field: {email_fields[0]}\n"
            if name_fields:
                analysis += f"Name field: {name_fields[0]}\n"
            
            return analysis
            
        except Exception as e:
            logger.error(f"Error analyzing Excel structure: {str(e)}")
            return f"Error analyzing Excel structure: {str(e)}"

